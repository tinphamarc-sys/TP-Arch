using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using TPArch.Core.Abstractions;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Module.Project.Services;
using TPArch.UI.Grids;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>
    /// Tab "Công trình" (spec docs/specs/project/README.md) — gọn: tầng đang vẽ, thông tin chung, TÓM TẮT tầng / lưới.
    /// Thiết lập tầng &amp; cao độ và lưới trục bằng bảng giữa màn hình (lệnh TPA_LEVELS_FORM / TPA_GRID_FORM, ghi thẳng vào bản vẽ).
    /// Thông tin chung sửa trên bản nháp (<see cref="IProjectDraft.Pending"/>), nút Lưu gửi TPA_PROJECT_SAVE.
    /// </summary>
    public sealed partial class ProjectViewModel : ObservableObject
    {
        private readonly IProjectDraft _service;
        private readonly ICommandSender _commands;
        private readonly LevelMarkLibrary _library;
        private MarkerOption? _selectedMarker;

        private ProjectModel _loaded = new ProjectModel();
        private bool _loading;
        private bool _isDirty;
        private string _message = string.Empty;
        private string _name = string.Empty;
        private string _address = string.Empty;
        private string _note = string.Empty;
        private string _owner = string.Empty;
        private string _code = string.Empty;
        private string _company = string.Empty;
        private string _author = string.Empty;
        private string _lead = string.Empty;
        private string _checker = string.Empty;
        private string _phase = string.Empty;
        private string _date = string.Empty;
        private LevelRowViewModel? _workingLevel;
        private ImageSource? _elevationPreview;

        internal ProjectViewModel(IProjectDraft service, ICommandSender commands, LevelMarkLibrary library)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _library = library ?? throw new ArgumentNullException(nameof(library));
            NewMarkerCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.LevelMarkNew));
            RemoveMarkerCommand = new RelayCommand(RemoveMarker, () => _selectedMarker != null && _selectedMarker.Block.Length > 0 && _selectedMarker.InLibrary);
            OpenLibraryCommand = new RelayCommand(OpenLibrary);
            _library.Saved += (sender, args) => LoadMarkers(_loaded.LevelMarkerBlock, _loaded.LevelMarkerScale);

            SaveCommand = new RelayCommand(Save, () => _isDirty);
            EditLevelsCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.LevelsForm));
            Templates = new TemplateLibraryViewModel(_commands);
            GridQuickCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.GridQuick));
            GridFromCurvesCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.GridFromCurves));
            GridSingleCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.GridSingle));
            LevelAxisCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.LevelAxis));
            GridLibrary = new GridLibraryViewModel(_commands);
            LevelSingleCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.LevelSingle));
            LevelScanCommand = new RelayCommand(() => _commands.Send(ProjectCommandNames.LevelScan));
            LevelLibrary = new LevelLibraryViewModel(_commands);

            _service.Changed += (sender, args) => OnServiceChanged();
            Reload(_service.GetCurrent());
            InitScenarios();
        }

        // ---------- Tầng đang vẽ ----------

        /// <summary>Các tầng từ trên xuống (chỉ đọc trên tab; sửa bằng bảng thiết lập).</summary>
        public ObservableCollection<LevelRowViewModel> Levels { get; } = new ObservableCollection<LevelRowViewModel>();

        /// <summary>Tầng đang vẽ — tường mới lấy chân tường = cos tầng, cao = tới đáy dầm tầng trên. Có hiệu lực ngay.</summary>
        public LevelRowViewModel? WorkingLevel
        {
            get => _workingLevel;
            set
            {
                if (!SetProperty(ref _workingLevel, value) || _loading || value is null)
                {
                    return;
                }

                MarkWorking();
                RefreshElevationPreview();
                OnPropertyChanged(nameof(WorkingText));
                _service.SetWorkingLevel(value.Id);
            }
        }

        public string WorkingText
        {
            get
            {
                if (_workingLevel is null)
                {
                    return string.Empty;
                }

                ProjectModel model = Current();
                BuildingLevel? level = model.Levels.FirstOrDefault(l => l.Id == _workingLevel.Id);
                if (level is null)
                {
                    return string.Empty;
                }

                double? wall = ProjectRules.WallHeight(model, level);
                string height = wall.HasValue ? $"cao tường mặc định {N(wall.Value)}" : "tầng trên cùng — cao tường theo tầng dưới";
                return $"Tường mới: chân tường {ProjectRules.FormatCos(level.Elevation)}, {height}.";
            }
        }

        // ---------- 1. Thông tin chung ----------

        public string Name
        {
            get => _name;
            set => Edit(ref _name, value ?? string.Empty);
        }

        public string Address
        {
            get => _address;
            set => Edit(ref _address, value ?? string.Empty);
        }

        /// <summary>Ghi chú dự án (nhiều dòng): cos ±0.000 ứng với cao độ tuyệt đối, giai đoạn, lưu ý chung…</summary>
        public string Note
        {
            get => _note;
            set => Edit(ref _note, value ?? string.Empty);
        }

        /// <summary>Mã dự án viết tắt — đặt tên block nhóm (ADR-0022); trống = rút từ tên công trình.</summary>
        public string Code
        {
            get => _code;
            set => Edit(ref _code, value ?? string.Empty);
        }

        /// <summary>Chủ đầu tư — tự điền vào khung tên.</summary>
        public string Owner
        {
            get => _owner;
            set => Edit(ref _owner, value ?? string.Empty);
        }

        /// <summary>Khung tên (kiểu C 15/12): Đơn vị thiết kế.</summary>
        public string Company
        {
            get => _company;
            set => Edit(ref _company, value ?? string.Empty);
        }

        /// <summary>Khung tên (kiểu C 15/12): Thiết kế (người).</summary>
        public string Author
        {
            get => _author;
            set => Edit(ref _author, value ?? string.Empty);
        }

        /// <summary>Khung tên (kiểu C 15/12): Chủ trì.</summary>
        public string Lead
        {
            get => _lead;
            set => Edit(ref _lead, value ?? string.Empty);
        }

        /// <summary>Khung tên (kiểu C 15/12): Kiểm tra.</summary>
        public string Checker
        {
            get => _checker;
            set => Edit(ref _checker, value ?? string.Empty);
        }

        /// <summary>Khung tên (kiểu C 15/12): Giai đoạn.</summary>
        public string Phase
        {
            get => _phase;
            set => Edit(ref _phase, value ?? string.Empty);
        }

        /// <summary>Khung tên (kiểu C 15/12): Ngày chung mọi khung tên (trống = ngày của từng khung).</summary>
        public string Date
        {
            get => _date;
            set => Edit(ref _date, value ?? string.Empty);
        }

        // ---------- 2. Tầng & cao độ (tóm tắt) ----------

        public string LevelsSummary
        {
            get
            {
                List<BuildingLevel> sorted = ProjectRules.Sorted(_loaded.Levels);
                if (sorted.Count == 0)
                {
                    return "Chưa có tầng.";
                }

                return $"{sorted.Count} tầng · {ProjectRules.FormatCos(sorted[0].Elevation)} → {ProjectRules.FormatCos(sorted[sorted.Count - 1].Elevation)}"
                    + $" · dầm {N(_loaded.DefaultBeamDepth)}";
            }
        }

        public ImageSource ElevationPreview => _elevationPreview ??=
            Views.ElevationPreview.RenderThumbnail(_loaded.Levels, _workingLevel?.Id);

        // ---------- 3. Lưới đã lưu ★ (V4-3) ----------

        /// <summary>Thẻ lưới người dùng đã ★ Lưu (thư viện cá nhân trên máy), sắp theo tên — bấm thẻ = đặt lưới đó.</summary>
        public GridLibraryViewModel GridLibrary { get; }

        /// <summary>Cao độ đã lưu ★ (thẻ trên tab Trục &amp; Cos — 13/12, như lưới đã lưu).</summary>
        public LevelLibraryViewModel LevelLibrary { get; }

        // ---------- 4. Khung nhìn & ký hiệu cos ----------

        public ObservableCollection<MarkerOption> Markers { get; } = new ObservableCollection<MarkerOption>();

        /// <summary>Ký hiệu cos của công trình: mẫu tool hoặc ký hiệu tự vẽ trong thư viện cá nhân. Đổi → Lưu để áp dụng.</summary>
        public MarkerOption? SelectedMarker
        {
            get => _selectedMarker;
            set
            {
                if (!SetProperty(ref _selectedMarker, value) || _loading || value is null)
                {
                    return;
                }

                _loaded.LevelMarkerBlock = value.Block;
                _loaded.LevelMarkerScale = value.Scale;
                IsDirty = true;
                _service.Pending = BuildModel();
            }
        }


        /// <summary>Ký hiệu tag đang dùng (tab Chú thích) — module gán; null khi không có module Cài đặt.</summary>
        public TagTilesViewModel? TagTiles { get; internal set; }

        public ICommand NewMarkerCommand { get; }

        public ICommand RemoveMarkerCommand { get; }

        public ICommand OpenLibraryCommand { get; }

        // ---------- Trạng thái ----------

        public bool IsDirty
        {
            get => _isDirty;
            private set
            {
                if (SetProperty(ref _isDirty, value))
                {
                    RelayCommand.RaiseCanExecuteChanged(); // icon Lưu sáng khi có thay đổi chưa lưu
                }
            }
        }

        public string Message
        {
            get => _message;
            private set => SetProperty(ref _message, value);
        }

        public ICommand SaveCommand { get; }


        public ICommand EditLevelsCommand { get; }

        /// <summary>Template dự án trên máy (V5): danh sách + Lưu / Nhập / Gốc / Trước lần nạp.</summary>
        public TemplateLibraryViewModel Templates { get; }

        /// <summary>Vẽ lưới: bảng gọn → bấm điểm gốc → một lưới riêng (V4-2).</summary>
        public ICommand GridQuickCommand { get; }

        /// <summary>Quét lưới từ nét CAD → một lưới riêng.</summary>
        public ICommand GridFromCurvesCommand { get; }

        /// <summary>Trục đơn: bấm điểm đầu → điểm cuối = một trục tự do (13/12).</summary>
        public ICommand GridSingleCommand { get; }

        /// <summary>Vẽ cao độ: bảng gọn → bấm 2 điểm, mỗi tầng một nét + ký hiệu cos (V4-4, bảng gọn 13/12).</summary>
        public ICommand LevelAxisCommand { get; }

        /// <summary>Cos đơn: bấm 2 điểm = một nét cos riêng (13/12).</summary>
        public ICommand LevelSingleCommand { get; }

        /// <summary>Quét cao độ từ nét CAD (chọn layer, xuyên block / xref — 13/12).</summary>
        public ICommand LevelScanCommand { get; }

        /// <summary>Bản nháp: khung đã nạp (kèm ký hiệu cos đang chọn) + thông tin chung đang hiện trên tab.</summary>
        internal ProjectModel BuildModel()
        {
            ProjectModel model = _loaded.Clone();
            model.Info.Name = _name.Trim();
            model.Info.Address = _address.Trim();
            model.Info.Note = _note.Trim();
            model.Info.Owner = _owner.Trim();
            model.Info.Code = _code.Trim();
            model.Info.Company = _company.Trim();
            model.Info.Author = _author.Trim();
            model.Info.Lead = _lead.Trim();
            model.Info.Checker = _checker.Trim();
            model.Info.Phase = _phase.Trim();
            model.Info.Date = _date.Trim();
            model.CurrentLevelId = _workingLevel?.Id ?? model.CurrentLevelId;
            return model;
        }

        private ProjectModel Current()
        {
            ProjectModel model = _loaded.Clone();
            model.CurrentLevelId = _workingLevel?.Id ?? model.CurrentLevelId;
            return model;
        }

        private void OnServiceChanged()
        {
            LoadScenarioOptions();
            ProjectModel? pending = _service.Pending;
            if (pending is null)
            {
                // Vừa lưu / đổi bản vẽ / tab đang khớp bản vẽ → nạp lại toàn bộ.
                Reload(_service.GetCurrent());
                return;
            }

            // Đang sửa dở thông tin chung: nhận tầng / lưới mới (bảng thiết lập vừa ghi), giữ phần đang gõ.
            Reload(pending, keepInfo: true);
        }

        private void Reload(ProjectModel project, bool keepInfo = false)
        {
            _loading = true;
            try
            {
                _loaded = project.Clone();
                if (!keepInfo)
                {
                    _name = project.Info.Name;
                    _address = project.Info.Address;
                    _note = project.Info.Note;
                    _owner = project.Info.Owner;
                    _code = project.Info.Code;
                    _company = project.Info.Company;
                    _author = project.Info.Author;
                    _lead = project.Info.Lead;
                    _checker = project.Info.Checker;
                    _phase = project.Info.Phase;
                    _date = project.Info.Date;
                    _isDirty = false;
                    RelayCommand.RaiseCanExecuteChanged();
                    Message = string.Empty;
                }

                Levels.Clear();
                foreach (BuildingLevel level in ProjectRules.Sorted(project.Levels).AsEnumerable().Reverse())
                {
                    Levels.Add(new LevelRowViewModel(level, () => { }));
                }

                LevelRowViewModel.FillComputed(Levels, project);
                LoadMarkers(project.LevelMarkerBlock, project.LevelMarkerScale); // bản nháp (nếu có) đã chứa ký hiệu đang chọn

                _workingLevel = Levels.FirstOrDefault(r => r.Id == project.CurrentLevelId) ?? Levels.LastOrDefault();
                MarkWorking();
                _elevationPreview = null;
            }
            finally
            {
                _loading = false;
            }

            OnPropertyChanged(string.Empty);
        }

        private void Save()
        {
            ProjectModel model = BuildModel();
            IReadOnlyList<string> errors = ProjectRules.Validate(model);
            if (errors.Count > 0)
            {
                Message = "Chưa lưu được:\n• " + string.Join("\n• ", errors);
                return;
            }

            Message = string.Empty;
            _service.Pending = model;
            _commands.Send(ProjectCommandNames.Save);
        }

        private void LoadMarkers(string block, double scale)
        {
            bool wasLoading = _loading;
            _loading = true;
            try
            {
                Markers.Clear();
                Markers.Add(new MarkerOption("Mẫu của tool (▽ + cos)", string.Empty, 0, inLibrary: false));
                foreach (LevelMarkSymbol symbol in _library.Load().Items)
                {
                    Markers.Add(new MarkerOption(symbol.Name, symbol.Block, symbol.DrawnScale, inLibrary: true));
                }

                MarkerOption? current = Markers.FirstOrDefault(m => string.Equals(m.Block, block ?? string.Empty, StringComparison.OrdinalIgnoreCase));
                if (current is null)
                {
                    // Block có trong bản vẽ nhưng không có trong thư viện của máy này (bản vẽ người khác gửi).
                    current = new MarkerOption(block + " (trong bản vẽ)", block!, scale, inLibrary: false);
                    Markers.Add(current);
                }

                _selectedMarker = current;
            }
            finally
            {
                _loading = wasLoading;
            }

            OnPropertyChanged(nameof(SelectedMarker));
        }

        private void RemoveMarker()
        {
            if (_selectedMarker is null || !_selectedMarker.InLibrary)
            {
                return;
            }

            string block = _selectedMarker.Block;
            _library.Remove(block); // Saved → nạp lại danh sách; bản vẽ đang dùng vẫn giữ block bên trong
            Message = $"Đã xóa ký hiệu khỏi thư viện. Bản vẽ đã dùng vẫn giữ ký hiệu đó.";
        }

        private void OpenLibrary()
        {
            try
            {
                System.IO.Directory.CreateDirectory(_library.Folder);
                System.Diagnostics.Process.Start("explorer.exe", "\"" + _library.Folder + "\"");
            }
            catch (Exception ex)
            {
                Message = "Không mở được thư mục thư viện: " + ex.Message;
            }
        }

        private void MarkWorking()
        {
            foreach (LevelRowViewModel row in Levels)
            {
                row.IsWorking = ReferenceEquals(row, _workingLevel);
            }
        }

        private void RefreshElevationPreview()
        {
            _elevationPreview = null;
            OnPropertyChanged(nameof(ElevationPreview));
        }

        private void Edit<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
        {
            if (!SetProperty(ref field, value, name) || _loading)
            {
                return;
            }

            IsDirty = true;
            _service.Pending = BuildModel();
        }

        private static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>Một lựa chọn ký hiệu cos trên tab.</summary>
    public sealed class MarkerOption
    {
        public MarkerOption(string name, string block, double scale, bool inLibrary)
        {
            Name = name;
            Block = block ?? string.Empty;
            Scale = scale;
            InLibrary = inLibrary;
        }

        public string Name { get; }

        /// <summary>Tên block; rỗng = mẫu của tool.</summary>
        public string Block { get; }

        public double Scale { get; }

        public bool InLibrary { get; }

        public override string ToString() => Name;
    }
}
