using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.UI.Mvvm;

namespace TPArch.UI.Grids
{
    /// <summary>
    /// Bảng lưới v2 (spec grid-v2 mục Giao diện 1, G2): trái = danh sách dòng (nhóm + trục lẻ) + nút thêm + mẫu nhanh; giữa = thông số dòng đang
    /// chọn (gõ rồi Enter / Áp); phải = xem trước + Kiểm tra lưới. Mọi tính toán ở Core <see cref="GridTable"/> / <see cref="GridLint"/>.
    /// </summary>
    public sealed class GridDialogViewModel : ObservableObject
    {
        private readonly GridLayoutOptions _options;
        private GridSystem _system;
        private GridRowViewModel? _selectedRow;
        private GridIssueViewModel? _selectedIssue;
        private GridTemplate? _selectedTemplate;
        private readonly IGridTemplateStore? _templateStore;
        private string _newTemplateName = string.Empty;
        private string _error = string.Empty;
        private string _message = string.Empty;
        private ImageSource? _preview;
        private bool _warningsSeen;
        private bool _reloading;
        private Rect _previewBounds = Rect.Empty;
        private readonly HashSet<string> _skippedMerges = new HashSet<string>(StringComparer.Ordinal);
        private GridMergeSuggestion? _merge;

        /// <param name="initial">Lưới chung (toạ độ lưới).</param>
        /// <param name="isEdit">Đã có block lưới trong bản vẽ (OK = cập nhật) hay chưa (OK = chọn điểm gốc).</param>
        /// <param name="fromCurves">Mở từ Nét CAD → trục: lưới đặt đúng chỗ nét, không hỏi điểm gốc.</param>
        /// <param name="templates">Mẫu lưới cá nhân (G7); null = <see cref="FileGridTemplateStore.Default"/>.</param>
        /// <param name="canPickCurves">Hiện nút "＋ Thêm từ nét CAD…" (G8 — bản vẽ đã có lưới để đặt hệ trục mới lên).</param>
        /// <param name="selectId">Dòng chọn sẵn khi mở (vd. nhóm vừa thêm từ nét CAD); null = dòng đầu.</param>
        public GridDialogViewModel(GridSystem initial, bool isEdit, GridTolerances? tolerances = null, bool fromCurves = false, string? note = null,
            IGridTemplateStore? templates = null, bool canPickCurves = false, string? selectId = null)
        {
            CanPickCurves = canPickCurves;
            _templateStore = templates ?? FileGridTemplateStore.Default;
            ReloadTemplates(null);
            _system = (initial ?? throw new ArgumentNullException(nameof(initial))).Clone();
            _options = new GridLayoutOptions { Tolerances = tolerances ?? new GridTolerances() };
            IsEdit = isEdit;
            FromCurves = fromCurves;
            Note = note ?? string.Empty;

            AddParallelCommand = new RelayCommand(() => Add(GridTable.AddParallel(_system)));
            AddRadialCommand = new RelayCommand(() => Add(GridTable.AddRadial(_system)));
            AddConcentricCommand = new RelayCommand(() => Add(GridTable.AddConcentric(_system)));
            AddOffsetAxisCommand = new RelayCommand(() => Add(GridTable.AddOffsetAxis(_system, _selectedRow?.AxisIds.FirstOrDefault())));
            AddPivotAxisCommand = new RelayCommand(() => Add(GridTable.AddPivotAxis(_system)));
            RemoveCommand = new RelayCommand(RemoveSelected, () => _selectedRow != null);
            ApplyTemplateCommand = new RelayCommand(ApplyTemplate, () => _selectedTemplate != null);
            SaveTemplateCommand = new RelayCommand(SaveTemplate, () => _templateStore != null && _system.Axes.Count > 0);
            DeleteTemplateCommand = new RelayCommand(DeleteTemplate, () => _selectedTemplate?.IsPersonal == true);
            CheckCommand = new RelayCommand(() => RunCheck(showOk: true));
            PreviewClickCommand = new RelayCommand(p => PickInPreview(p));
            MergeCommand = new RelayCommand(MergeSuggested, () => _merge != null);
            SkipMergeCommand = new RelayCommand(() =>
            {
                if (_merge != null)
                {
                    _skippedMerges.Add(MergeKey(_merge));
                    RefreshMerge();
                }
            });

            ReloadRows(selectId ?? _system.Groups.Select(g => g.Id).FirstOrDefault() ?? _system.Axes.Select(a => a.Id).FirstOrDefault());
        }

        /// <summary>G8: nút "＋ Thêm từ nét CAD…" — bảng đóng tạm để chọn nét trên bản vẽ, lệnh mở lại với hệ trục mới thêm vào cuối danh sách.</summary>
        public bool CanPickCurves { get; }

        /// <summary>
        /// Lưới đang sửa (bản sao, áp cả dòng đang gõ dở) để lệnh thêm hệ trục từ nét CAD rồi mở lại bảng; dòng gõ dở bị lỗi → null (lỗi hiện dưới dòng).
        /// Không chạy Kiểm tra lưới (chạy khi OK).
        /// </summary>
        public GridSystem? TakeDraft()
        {
            if (_selectedRow?.IsDirty == true && !Apply(_selectedRow))
            {
                return null;
            }

            return _system.Clone();
        }

        public bool IsEdit { get; }

        public bool FromCurves { get; }

        public string Title => FromCurves ? "Nét CAD → trục" : IsEdit ? "Sửa lưới trục" : "Vẽ lưới trục";

        /// <summary>Nút chính chân bảng (một nút, nguyên tắc 19): sửa lưới có sẵn = Lưu; lưới mới = Đặt lưới (chọn điểm gốc); từ nét CAD = Vẽ lưới.</summary>
        public string OkText => FromCurves ? "Vẽ lưới" : IsEdit ? "Lưu" : "Đặt lưới";

        public string OkTip => FromCurves ? "Vẽ lưới đúng chỗ nét" : IsEdit ? "Lưu lưới, cập nhật bản vẽ" : "Lưu lưới, chọn điểm gốc";

        /// <summary>Dòng nhắc chân bảng (lỗi thay chỗ).</summary>
        public string FooterHint => IsEdit && !FromCurves ? "Lưu = ghi lưới vào bản vẽ. Lưu thành mẫu = dùng lại ở bản vẽ khác." : "Lưu thành mẫu = dùng lại ở bản vẽ khác.";

        /// <summary>Ghi chú đầu bảng (vd. kết quả gợi ý nhóm từ nét CAD).</summary>
        public string Note { get; }

        public bool HasNote => Note.Length > 0;

        public ObservableCollection<GridRowViewModel> Rows { get; } = new ObservableCollection<GridRowViewModel>();

        public GridRowViewModel? SelectedRow
        {
            get => _selectedRow;
            set
            {
                if (_reloading || ReferenceEquals(value, _selectedRow))
                {
                    return; // đang dựng lại danh sách (ListBox tự đặt SelectedItem = null khi xóa dòng) — không áp lại dòng cũ
                }

                if (_selectedRow?.IsDirty == true)
                {
                    string? keep = value?.Id;
                    if (!Apply(_selectedRow))
                    {
                        OnPropertyChanged(); // sửa dở bị lỗi: ở lại dòng này để sửa tiếp
                        return;
                    }

                    value = Rows.FirstOrDefault(r => r.Id == keep);
                }

                _selectedRow = value;
                OnPropertyChanged();
                Redraw();
            }
        }

        /// <summary>Mẫu có sẵn + mẫu cá nhân (★, G7).</summary>
        public ObservableCollection<GridTemplate> Templates { get; } = new ObservableCollection<GridTemplate>();

        /// <summary>Tên để lưu lưới đang sửa thành mẫu cá nhân.</summary>
        public string NewTemplateName
        {
            get => _newTemplateName;
            set => SetProperty(ref _newTemplateName, value ?? string.Empty);
        }

        public ICommand SaveTemplateCommand { get; }

        public ICommand DeleteTemplateCommand { get; }

        public GridTemplate? SelectedTemplate
        {
            get => _selectedTemplate;
            set => SetProperty(ref _selectedTemplate, value);
        }

        public ObservableCollection<GridIssueViewModel> Issues { get; } = new ObservableCollection<GridIssueViewModel>();

        public GridIssueViewModel? SelectedIssue
        {
            get => _selectedIssue;
            set
            {
                if (SetProperty(ref _selectedIssue, value))
                {
                    Redraw();
                }
            }
        }

        public double Overhang
        {
            get => _system.Overhang;
            set
            {
                double v = Math.Max(0, value);
                if (Math.Abs(v - _system.Overhang) < 1e-9)
                {
                    return;
                }

                _system.Overhang = v;
                foreach (GridAxisDef axis in _system.Axes)
                {
                    axis.StartOverhang = axis.EndOverhang = null; // người dùng tự đặt đoạn thò → bỏ đoạn thò riêng từng phía do dim tự động chỉnh
                }

                OnPropertyChanged();
                Changed();
            }
        }

        public bool BubbleBothEnds
        {
            get => _system.BubbleBothEnds;
            set
            {
                if (_system.BubbleBothEnds != value)
                {
                    _system.BubbleBothEnds = value;
                    _system.BubbleSides = null; // ô cả lưới = đặt lại bóng theo phía (mini panel trục) — trục bóng riêng giữ
                    OnPropertyChanged();
                    Changed();
                }
            }
        }

        /// <summary>G6: sửa lưới → cột / dầm / tường đã gắn dời theo (tắt = cấu kiện luôn đứng yên).</summary>
        public bool FollowComponents
        {
            get => _system.FollowComponents;
            set
            {
                if (_system.FollowComponents != value)
                {
                    _system.FollowComponents = value;
                    OnPropertyChanged();
                }
            }
        }

        public string Error
        {
            get => _error;
            private set => SetProperty(ref _error, value);
        }

        /// <summary>Thông báo sau lần sửa gần nhất (vd. trục gắn vào trục bị bớt — giữ nguyên chỗ).</summary>
        public string Message
        {
            get => _message;
            private set => SetProperty(ref _message, value);
        }

        public string Summary => GridTable.Summary(_system, GridLayout.Compute(_system, _options));

        public ImageSource Preview
        {
            get
            {
                if (_preview is null)
                {
                    _preview = GridPreview.Render(
                        _system,
                        (IReadOnlyCollection<string>?)_selectedIssue?.AxisIds ?? _selectedRow?.AxisIds,
                        _selectedIssue?.Location,
                        _options.Tolerances);
                    _previewBounds = _preview is DrawingImage drawing ? drawing.Drawing.Bounds : Rect.Empty;
                }

                return _preview;
            }
        }

        /// <summary>Gợi ý gộp trục lẻ đang hiện ("3 trục song song 90° — 2x3600 — gộp thành nhóm?"); rỗng = không có.</summary>
        public string MergeText => _merge is null ? string.Empty : _merge.Description + " — gộp thành nhóm?";

        public bool HasMerge => _merge != null;

        /// <summary>Bấm vào ảnh xem trước (điểm chuẩn hóa 0..1) → chọn dòng của trục gần nhất.</summary>
        public ICommand PreviewClickCommand { get; }

        public ICommand MergeCommand { get; }

        public ICommand SkipMergeCommand { get; }

        public ICommand AddParallelCommand { get; }

        public ICommand AddRadialCommand { get; }

        public ICommand AddConcentricCommand { get; }

        public ICommand AddOffsetAxisCommand { get; }

        public ICommand AddPivotAxisCommand { get; }

        public ICommand RemoveCommand { get; }

        public ICommand ApplyTemplateCommand { get; }

        public ICommand CheckCommand { get; }

        /// <summary>
        /// Kiểm tra lưới rồi gom kết quả (bản sao); lỗi → null (lý do ở <see cref="Error"/> + danh sách). Còn cảnh báo → lần bấm đầu chỉ hiện danh sách,
        /// bấm OK lần nữa mới lưu.
        /// </summary>
        public GridSystem? TryBuild()
        {
            if (_selectedRow?.IsDirty == true && !Apply(_selectedRow))
            {
                return null;
            }

            List<GridIssue> issues = RunCheck(showOk: false);
            int errors = issues.Count(i => i.IsError);
            if (errors > 0)
            {
                Error = $"Lưới còn {errors} lỗi (danh sách Kiểm tra lưới) — sửa rồi bấm " + OkText + ".";
                return null;
            }

            if (issues.Count > 0 && !_warningsSeen)
            {
                _warningsSeen = true;
                Error = $"Lưới có {issues.Count} cảnh báo (danh sách Kiểm tra lưới) — xem lại, bấm " + OkText + " lần nữa để vẫn lưu.";
                return null;
            }

            Error = string.Empty;
            return _system.Clone();
        }

        /// <summary>Áp dòng đang sửa. Lỗi → lỗi hiện dưới dòng, lưới không đổi.</summary>
        internal bool Apply(GridRowViewModel row)
        {
            GridTableResult result = GridTable.Apply(_system, row.ToRow(), _options);
            if (!result.Ok)
            {
                row.Error = string.Join(" ", result.Errors);
                return false;
            }

            Accept(result, row.Id);
            return true;
        }

        private void Add(GridTableResult result)
        {
            if (_selectedRow?.IsDirty == true)
            {
                _selectedRow.Revert();
            }

            if (!result.Ok)
            {
                Error = string.Join(" ", result.Errors);
                return;
            }

            Accept(result, result.NewRowId);
        }

        private void RemoveSelected()
        {
            if (_selectedRow is null)
            {
                return;
            }

            int index = Rows.IndexOf(_selectedRow);
            GridTableResult result = GridTable.Remove(_system, _selectedRow.Id, _options);
            _system = result.System;
            Message = string.Join(" ", result.Messages);
            List<GridTableRow> rows = GridTable.Rows(_system);
            ReloadRows(rows.Count == 0 ? null : rows[Math.Min(Math.Max(index, 0), rows.Count - 1)].Id);
        }

        /// <summary>Lưu lưới đang sửa thành mẫu cá nhân (cùng tên → thay).</summary>
        private void SaveTemplate()
        {
            if (_templateStore is null)
            {
                return;
            }

            try
            {
                PersonalGridLibrary library = _templateStore.Load();
                string name = NewTemplateName.Trim().Length > 0 ? NewTemplateName.Trim() : library.SuggestName(_system); // trống = tự đặt tên theo số trục
                string? error = library.Save(name, _system);
                if (error != null)
                {
                    Message = error;
                    return;
                }

                _templateStore.Save(library);
                ReloadTemplates(PersonalGridLibrary.Marker + name);
                NewTemplateName = string.Empty;
                Message = $"Đã lưu mẫu {PersonalGridLibrary.Marker}{name} — chọn ở Mẫu lưới trong mọi bản vẽ.";
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                Message = "Không lưu được mẫu: " + ex.Message;
            }
        }

        private void DeleteTemplate()
        {
            if (_templateStore is null || _selectedTemplate?.IsPersonal != true)
            {
                return;
            }

            try
            {
                string name = PersonalGridLibrary.NameOf(_selectedTemplate);
                PersonalGridLibrary library = _templateStore.Load();
                if (library.Remove(name))
                {
                    _templateStore.Save(library);
                }

                ReloadTemplates(null);
                Message = $"Đã xóa mẫu cá nhân \"{name}\".";
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                Message = "Không xóa được mẫu: " + ex.Message;
            }
        }

        private void ReloadTemplates(string? select)
        {
            Templates.Clear();
            foreach (GridTemplate template in GridTemplates.All.Concat(_templateStore?.Load().ToTemplates() ?? new List<GridTemplate>()))
            {
                Templates.Add(template);
            }

            SelectedTemplate = select is null ? null : Templates.FirstOrDefault(t => t.Name == select);
        }

        private void ApplyTemplate()
        {
            if (_selectedTemplate is null)
            {
                return;
            }

            GridSystem fresh = _selectedTemplate.Build();
            fresh.Overhang = _system.Overhang;
            fresh.CopyBubbles(_system);
            fresh.FollowComponents = _system.FollowComponents;
            _system = fresh;
            Message = $"Đã dùng mẫu \"{_selectedTemplate.Name}\" — sửa từng dòng cho đúng công trình (Hủy = giữ lưới cũ).";
            ReloadRows(_system.Groups.Select(g => g.Id).FirstOrDefault());
        }

        private void Accept(GridTableResult result, string? selectId)
        {
            _system = result.System;
            Message = string.Join(" ", result.Messages);
            Error = string.Empty;
            ReloadRows(selectId);
        }

        private void ReloadRows(string? selectId)
        {
            _reloading = true;
            try
            {
                Rows.Clear();
                foreach (GridTableRow row in GridTable.Rows(_system))
                {
                    Rows.Add(new GridRowViewModel(this, row));
                }
            }
            finally
            {
                _reloading = false;
            }

            _selectedRow = Rows.FirstOrDefault(r => r.Id == selectId) ?? Rows.FirstOrDefault();
            OnPropertyChanged(nameof(SelectedRow));
            OnPropertyChanged(nameof(Overhang));
            OnPropertyChanged(nameof(BubbleBothEnds));
            OnPropertyChanged(nameof(FollowComponents));
            _warningsSeen = false;
            if (Issues.Count > 0)
            {
                RunCheck(showOk: false); // danh sách lỗi đang mở → cập nhật theo lưới mới
            }

            RefreshMerge();
            Changed();
        }

        private void PickInPreview(object? parameter)
        {
            if (!(parameter is Point uv) || _previewBounds.IsEmpty || _previewBounds.Width <= 0 || _previewBounds.Height <= 0)
            {
                return;
            }

            // Ảnh vẽ (x, −y) — đổi điểm bấm về toạ độ lưới.
            var at = new Vector2(_previewBounds.X + (uv.X * _previewBounds.Width), -(_previewBounds.Y + (uv.Y * _previewBounds.Height)));
            double radius = Math.Max(_previewBounds.Width, _previewBounds.Height) / 40;
            string? axisId = GridAxisEdits.NearestAxis(GridLayout.Compute(_system, _options), at, radius);
            GridRowViewModel? row = axisId is null ? null : Rows.FirstOrDefault(r => r.AxisIds.Contains(axisId));
            if (row != null)
            {
                SelectedIssue = null;
                SelectedRow = row;
            }
        }

        private void MergeSuggested()
        {
            if (_merge is null)
            {
                return;
            }

            GridTableResult result = GridTable.Merge(_system, _merge, _options);
            if (!result.Ok)
            {
                Error = string.Join(" ", result.Errors);
                return;
            }

            string? group = result.System.FindAxis(_merge.AxisIds[0])?.Group;
            Accept(result, group);
            Message = "Đã gộp thành nhóm — sửa khoảng / tên ở dòng nhóm mới.";
        }

        private void RefreshMerge()
        {
            _merge = GridTable.MergeSuggestions(_system, _options.Tolerances).FirstOrDefault(m => !_skippedMerges.Contains(MergeKey(m)));
            OnPropertyChanged(nameof(MergeText));
            OnPropertyChanged(nameof(HasMerge));
        }

        private static string MergeKey(GridMergeSuggestion merge) => string.Join("|", merge.AxisIds.OrderBy(id => id, StringComparer.Ordinal));

        private List<GridIssue> RunCheck(bool showOk)
        {
            List<GridIssue> issues = GridLint.Check(_system, GridLayout.Compute(_system, _options), _options.Tolerances);
            _selectedIssue = null;
            Issues.Clear();
            foreach (GridIssue issue in issues)
            {
                Issues.Add(new GridIssueViewModel(issue));
            }

            OnPropertyChanged(nameof(SelectedIssue));
            if (showOk)
            {
                Message = issues.Count == 0 ? "Kiểm tra lưới: không có lỗi." : $"Kiểm tra lưới: {issues.Count(i => i.IsError)} lỗi, {issues.Count(i => !i.IsError)} cảnh báo — bấm một dòng để xem chỗ đó trên hình.";
            }

            Redraw();
            return issues;
        }

        private void Changed()
        {
            OnPropertyChanged(nameof(Summary));
            Redraw();
        }

        private void Redraw()
        {
            _preview = null;
            OnPropertyChanged(nameof(Preview));
        }
    }

    /// <summary>Một dòng của bảng lưới (nhóm / trục lẻ) — chữ người dùng gõ; Enter / Áp → <see cref="GridTable.Apply"/>.</summary>
    public sealed class GridRowViewModel : ObservableObject
    {
        private readonly GridDialogViewModel _owner;
        private readonly GridTableRow _row;
        private string _anchor;
        private string _angle;
        private bool _stacksRight;
        private string _values;
        private string _names;
        private string _error = string.Empty;

        internal GridRowViewModel(GridDialogViewModel owner, GridTableRow row)
        {
            _owner = owner;
            _row = row;
            _anchor = row.AnchorText;
            _angle = row.AngleText;
            _stacksRight = row.StacksRight;
            _values = row.ValuesText;
            _names = row.NamesText;
            ApplyCommand = new RelayCommand(() => _owner.Apply(this));
            RevertCommand = new RelayCommand(Revert);
        }

        public string Id => _row.Id;

        public IReadOnlyList<string> AxisIds => _row.AxisIds;

        public GridRowKind Kind => _row.Kind;

        public string Title => _row.Title;

        public string KindLabel => Kind switch
        {
            GridRowKind.Parallel => "Nhóm song song",
            GridRowKind.Radial => "Nhóm quạt",
            GridRowKind.Concentric => "Nhóm cung",
            GridRowKind.OffsetAxis => "Trục phụ",
            GridRowKind.PivotAxis => "Trục lẻ",
            _ => "Trục cố định",
        };

        // Nhãn ngắn thẳng cột + đơn vị; ví dụ / cách gõ vào chú thích rê chuột (nguyên tắc 19 AGENTS.md "bảng giữa màn hình").
        public string AnchorLabel => Kind switch
        {
            GridRowKind.Concentric => "Tâm",
            GridRowKind.OffsetAxis => "Trục gốc",
            GridRowKind.PivotAxis => "Qua nút",
            _ => "Gắn tại",
        };

        public string AnchorTip => Kind switch
        {
            GridRowKind.Concentric => "Quạt 9 / nút D-5 / gốc / x, y",
            GridRowKind.OffsetAxis => "Tên trục gốc, vd. 2",
            GridRowKind.PivotAxis => "Nút D-5 / 2 + 1200 / gốc / x, y",
            _ => "Nút D-5 · cách trục 2 + 1200 · gốc · x, y",
        };

        public string AngleLabel => Kind switch
        {
            GridRowKind.Radial => "Phương đầu",
            GridRowKind.Concentric => "Góc cung",
            _ => "Phương",
        };

        public string AngleTip => Kind switch
        {
            GridRowKind.Radial => "Phương trục đầu tiên, vd. 90",
            GridRowKind.Concentric => "Đầu..cuối, vd. 0..90 — trống = theo quạt",
            _ => "90 = trục dọc, 0 = trục ngang",
        };

        public string ValuesLabel => Kind switch
        {
            GridRowKind.Radial => "Bước góc",
            GridRowKind.Concentric => "Bán kính",
            GridRowKind.OffsetAxis => "Cách",
            GridRowKind.FixedAxis => "Toạ độ",
            _ => "Nhịp",
        };

        public string ValuesUnit => Kind == GridRowKind.Radial ? "°" : Kind == GridRowKind.FixedAxis ? string.Empty : "mm";

        public string ValuesTip => Kind switch
        {
            GridRowKind.Radial => "Vd. 3x15 10 = 15°, 15°, 15°, 10°",
            GridRowKind.Concentric => "Vd. R6000 R8000; số không có R = cộng thêm",
            GridRowKind.OffsetAxis => "Dương = về phía trục sau",
            GridRowKind.FixedAxis => "Trục từ nét CAD — chỉ sửa tên",
            _ => "Vd. 3x3600 4500 = 3600, 3600, 3600, 4500",
        };

        public string NamesLabel => "Tên trục";

        public string NamesTip => _row.IsGroup
            ? "Một tên = đánh tiếp (6 → 6, 7, 8; E → E, F, G); nhiều tên = đúng các tên đó"
            : "Tên trục";

        public bool HasAnchor => Kind != GridRowKind.FixedAxis;

        public bool HasAngle => Kind == GridRowKind.Parallel || Kind == GridRowKind.Radial || Kind == GridRowKind.Concentric || Kind == GridRowKind.PivotAxis;

        public bool HasSide => Kind == GridRowKind.Parallel;

        public bool HasValues => Kind != GridRowKind.PivotAxis;

        public bool ValuesEditable => Kind != GridRowKind.FixedAxis;

        public string AnchorText
        {
            get => _anchor;
            set => Edit(ref _anchor, value);
        }

        public string AngleText
        {
            get => _angle;
            set => Edit(ref _angle, value);
        }

        /// <summary>Song song: các trục xếp sang phải theo phương trục (trục dọc hướng lên → sang phải).</summary>
        public bool StacksRight
        {
            get => _stacksRight;
            set
            {
                if (SetProperty(ref _stacksRight, value))
                {
                    _owner.Apply(this); // ô đánh dấu: áp ngay
                }
            }
        }

        public string ValuesText
        {
            get => _values;
            set => Edit(ref _values, value);
        }

        public string NamesText
        {
            get => _names;
            set => Edit(ref _names, value);
        }

        public string Error
        {
            get => _error;
            set => SetProperty(ref _error, value ?? string.Empty);
        }

        /// <summary>Đã gõ khác dữ liệu nhưng chưa áp.</summary>
        public bool IsDirty => _anchor != _row.AnchorText || _angle != _row.AngleText || _stacksRight != _row.StacksRight
            || _values != _row.ValuesText || _names != _row.NamesText;

        public ICommand ApplyCommand { get; }

        public ICommand RevertCommand { get; }

        internal GridTableRow ToRow()
        {
            GridTableRow row = _row.Clone();
            row.AnchorText = _anchor;
            row.AngleText = _angle;
            row.StacksRight = _stacksRight;
            row.ValuesText = _values;
            row.NamesText = _names;
            return row;
        }

        internal void Revert()
        {
            _anchor = _row.AnchorText;
            _angle = _row.AngleText;
            _stacksRight = _row.StacksRight;
            _values = _row.ValuesText;
            _names = _row.NamesText;
            Error = string.Empty;
            OnPropertyChanged(nameof(AnchorText));
            OnPropertyChanged(nameof(AngleText));
            OnPropertyChanged(nameof(StacksRight));
            OnPropertyChanged(nameof(ValuesText));
            OnPropertyChanged(nameof(NamesText));
        }

        private void Edit(ref string field, string? value)
        {
            if (SetProperty(ref field, value ?? string.Empty))
            {
                Error = string.Empty;
            }
        }
    }

    /// <summary>Một dòng của danh sách Kiểm tra lưới.</summary>
    public sealed class GridIssueViewModel
    {
        internal GridIssueViewModel(GridIssue issue)
        {
            Issue = issue;
        }

        public GridIssue Issue { get; }

        public string Text => (Issue.IsError ? "Lỗi: " : "Cảnh báo: ") + Issue.Message;

        public bool IsError => Issue.IsError;

        public IReadOnlyList<string> AxisIds => Issue.AxisIds;

        public Vector2? Location => Issue.Location;
    }
}
