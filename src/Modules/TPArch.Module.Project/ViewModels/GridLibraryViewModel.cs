using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using TPArch.Core.Abstractions;
using TPArch.Core.Grids;
using TPArch.Module.Project.Commands;
using TPArch.UI.Feedback;
using TPArch.UI.Grids;
using TPArch.UI.Mvvm;
using TPArch.UI.State;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một thẻ lưới đã lưu ★ trên tab Trục &amp; Cos: hình + tên + tóm tắt; bấm = đặt lưới, thùng rác = xóa khỏi thư viện.</summary>
    public sealed class SavedGridCard
    {
        private readonly GridSystem _grid;
        private ImageSource? _thumbnail;

        public SavedGridCard(string name, GridSystem grid, ICommand place, ICommand remove, bool pinned, ICommand pin)
        {
            Name = name;
            _grid = grid;
            Summary = GridTable.CardSummary(grid);
            PlaceCommand = place;
            RemoveCommand = remove;
            IsPinned = pinned;
            PinCommand = pin;
        }

        public string Name { get; }

        public string Summary { get; }

        public string Tip => $"Đặt lưới \"{Name}\" — {GridTable.Summary(_grid)}";

        /// <summary>Hình vẽ khi thẻ hiện lần đầu (không vẽ cả thư viện lúc mở tab — AGENTS mục 33).</summary>
        public ImageSource Thumbnail => _thumbnail ??= GridPreview.RenderCard(_grid);

        public ICommand PlaceCommand { get; }

        public ICommand RemoveCommand { get; }

        /// <summary>Ghim (kiểu C 15/12): hệ dùng chung — bảng Vẽ lưới / Vẽ cao độ mở sẵn mẫu này. Bấm lại = bỏ ghim.</summary>
        public bool IsPinned { get; }

        public ICommand PinCommand { get; }
    }

    /// <summary>
    /// Lưới đã lưu ★ (V4-3, spec docs/specs/ui/free-drawing.md): chỉ lưới người dùng bấm ★ Lưu trên mini panel lưới mới thành thẻ; sắp theo tên. Thư viện là file trên
    /// máy (%AppData%\TPArch\Grids, như mẫu lưới cá nhân G7) — dùng được ở mọi bản vẽ. Đọc lại khi lệnh ★ Lưu báo.
    /// </summary>
    public sealed class GridLibraryViewModel : ObservableObject
    {
        private readonly ICommandSender _commands;
        private readonly IGridTemplateStore _store;

        internal GridLibraryViewModel(ICommandSender commands, IGridTemplateStore? store = null)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _store = store ?? FileGridTemplateStore.Default;
            ProjectCommands.GridLibraryChanged += Reload;
            Reload();
        }

        public ObservableCollection<SavedGridCard> Cards { get; } = new ObservableCollection<SavedGridCard>();

        public bool IsEmpty => Cards.Count == 0;

        public void Reload()
        {
            Cards.Clear();
            PersonalGridLibrary library = _store.Load();
            string pinned = ToolState.GetString(GridQuickViewModel.KeyTemplate, string.Empty);
            foreach (PersonalGridTemplate template in library.Templates
                .OrderBy(t => pinned == PersonalGridLibrary.Marker + t.Name ? 0 : 1)
                .ThenBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                string name = template.Name;
                Cards.Add(new SavedGridCard(name, template.Grid,
                    new RelayCommand(() => Place(name)),
                    new RelayCommand(() => Remove(name)),
                    pinned == PersonalGridLibrary.Marker + name,
                    new RelayCommand(() => Pin(name))));
            }

            OnPropertyChanged(nameof(IsEmpty));
        }

        /// <summary>Ghim = mẫu mặc định của bảng Vẽ (cùng khóa nhớ "mẫu lần trước" của bảng đó); bấm lại = bỏ ghim.</summary>
        private void Pin(string name)
        {
            string label = PersonalGridLibrary.Marker + name;
            ToolState.SetString(GridQuickViewModel.KeyTemplate, ToolState.GetString(GridQuickViewModel.KeyTemplate, string.Empty) == label ? string.Empty : label);
            Reload();
        }

        private void Place(string name)
        {
            ProjectCommands.PendingGridTemplate = name;
            _commands.Send(ProjectCommandNames.GridPlace);
        }

        private void Remove(string name)
        {
            PersonalGridLibrary library = _store.Load();
            if (!library.Remove(name))
            {
                Reload();
                return;
            }

            _store.Save(library);
            Toasts.Success($"Đã xóa lưới \"{name}\" khỏi lưới đã lưu (lưới trên bản vẽ giữ nguyên)");
            Reload();
        }
    }
}
